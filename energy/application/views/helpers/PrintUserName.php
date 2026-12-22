<?php

require_once 'Zend/Controller/Front.php';

class Zend_View_Helper_PrintUserName
{
    public function printUserName()
    {
        /* if (!is_array($tree) || empty($tree))
            return '';
        
        $html = '<ul>';
        $baseurl = Zend_Controller_Front::getInstance()->getBaseUrl() . '/department/show/name/';
        foreach ($tree as $dep) {
            $html .= '<li><a href="' . $baseurl . urlencode($dep->getName()) . '">' . htmlspecialchars($dep->getName()) . '</a>';
            
            $children = $dep->getChildDepts();
            if (!empty($children))
                $html .= $this->printDepartmentTree($children);
            
            $html .= "</li>\n";
        } */
        //$authNamespace = new Zend_Session_Namespace('Zend_Auth');
	//Zend_Debug::dump(Zend_Auth::getInstance()->getIdentity(),'hhh');
        $html = Zend_Auth::getInstance()->getIdentity();//." 1112  ".$authNamespace->user;
    
    
        return $html;
    }

}