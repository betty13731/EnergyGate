<?php
class Model_ListInq extends Zend_Db_Table
{

    protected $_name = 'inquirys';
 

    public function fetchEntries()
    {
        $sql = $this->select()->from(array($this->_name))->order('inquiry_datetimestamp DESC');
	return  $this->fetchAll($sql);
    }

    public function getMaxEntrie()
    {
      /*
        select MAX(inquiry_datetimestamp) from inquirys
	*/
        $sql = $this->select()->from(array($this->_name),'MAX(inquiry_datetimestamp)');
	//echo $sql->__toString(); 
	//Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
        //return $this->getAdapter()->query($sql)->fetchAll();
	return  $this->fetchRow($sql);
    }
}